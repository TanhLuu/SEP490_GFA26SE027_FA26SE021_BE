# BizConnect Notification Service

Notification sở hữu Platform email configuration, provider metadata, template/version, rendering, SMTP transport và DeliveryAttempt. IAM sở hữu Account, token hashing/expiry/single-use, password reset, invitation acceptance và role assignment. Hai service trao đổi HTTP; không truy vấn database hoặc ProjectReference production của nhau.

Email core đã triển khai cho EMAIL_VERIFICATION, PASSWORD_RESET và ASSOCIATION_STAFF_INVITATION. **External SMTP: BLOCKED — CREDENTIAL NOT SUPPLIED; mailbox receipt NOT VERIFIED.** Frontend action routes chưa có trong repository; không có browser-click evidence. Test SMTP dùng transport/session kiểm soát, không kết nối Internet.

## Cấu trúc và database

.NET8; solution độc lập gồm Domain, Application, Infrastructure, API, UnitTests và IntegrationTests. Application phụ thuộc IEmailTransport; Infrastructure triển khai MailKit4.18.1, EF Core8.0.11/Npgsql8.0.8 và PostgreSQL. Tests độc lập dùng controlled IAM HTTP responses và producer requests; không tham chiếu implementation/test project IAM. IAM caller adapter được triển khai riêng trong IAM Infrastructure, giao tiếp private REST không ProjectReference/DB access. [IAM→Notification runbook](../../docs/IAM-NOTIFICATION-EMAIL-INTEGRATION.md) ghi deployment keys, active-version prerequisites, Web action contract và local SMTP evidence.

Database `notification_db`, application user `notification_user`, **13 business tables /4 migrations /8 internal FKs /51 CHECKs**. Không cross-service FK. __EFMigrationsHistory là metadata.

Tables: notification_topic, notification_template, notification_template_version, notification, notification_recipient, notification_preference, device_token, notification_provider, email_configuration, delivery_attempt, notification_schedule, inbox_message, outbox_message.

Migrations: InitialNotificationBaseline, TemplateVersionActivation, InvitationRecipientWithoutAccount, RemoveTemplateLocale. Migration thứ ba cho Account ID nullable đối với invitation trước khi có Account và thêm partial unique index. Migration thứ tư xóa locale, thay unique indexes và cập nhật trigger bảo vệ lịch sử; không thêm bảng, không sửa nội dung mẫu. Không tự migrate/recreate DB khi startup.

Seed reference/development có flag riêng; Development seed chỉ chạy Development. Create-missing-only, atomic, concurrency-safe và không overwrite chỉnh sửa. Public seed:4 topics/4 templates/5 versions/1 INACTIVE provider, không credential/config/attempt; versions chưa active. Cấu hình mới INACTIVE; explicit admin activation bật config/default và provider PLATFORM_SMTP. Activation không kiểm chứng SMTP. Deactivation giữ row/credential/provider metadata nhưng chặn delivery.

## Authorization và delivery

Admin API chỉ cho **SYSTEM SUPER_ADMIN @ PLATFORM**. Browser gửi IAM access JWT; Notification tra GET /api/accounts/me và GET /api/accounts/me/permissions?scopeType=PLATFORM mỗi lần, không cache role authority. Anonymous/invalid401; AA/BO/CUSTOM/no-role403; IAM unavailable/timeout/malformed503 IAM_IDENTITY_UNAVAILABLE. Không X-Role/body role/email allow-list/bypass.

POST /api/internal/email-deliveries ẩn khỏi public Swagger, chỉ nhận dedicated IAM service credential ngoài source/DB. Key IDs cho rotation overlap; bỏ key cũ thì request tiếp theo bị từ chối. Constant-time comparison; user JWT/service-name header không thay credential. HTTPS bắt buộc ngoài Development.

Pipeline: validate controlled request → ACTIVE persisted config/provider → ACTIVE EMAIL template version → safe in-memory rendering → PostgreSQL durable claim → SMTP → safe attempt status. Host/port/security/auth/user/From/Reply-To/subject/body đều từ DB; admin edits có hiệu lực ở lần mới tiếp theo, không rebuild/restart/migration. Không subject/body fallback; template và delivery không có locale.

Renderer chỉ replacement {{variable}}, không expressions/eval/reflection. Unknown/duplicate/null/missing/unresolved variables bị chặn; text HTML-encoded, ActionUrl HTTPS được kiểm tra và encoded khi vào HTML. Passive markup/context rules và output bounds được áp dụng. IAM invitation dùng inviterDisplayName/roleName; associationName legacy cần nguồn authoritative nếu template vẫn tham chiếu. Tạo/activate version thích hợp, không overwrite history.

Không persist recipient email, raw action token/URL, rendered subject/body, SMTP plaintext, service credential hoặc JWT. Notification Title/Body null; recipient Account ID là logical reference, nullable chỉ cho pre-account invitation; Attempt giữ IDs/channel/status/time/closed error code. Inbox/Outbox không chứa retry token payload. SENT nghĩa SMTP accepted, không phải inbox delivered.

Short PostgreSQL advisory transaction claim bảo vệ concurrent requestId qua application port; SMTP chạy sau khi nhả lock. SENT/PENDING/FAILED replay không resend; changed account/template409. Crash/network ambiguity có thể giữ PENDING; không globally exactly-once hoặc durable raw-token retry. Source phải phát hành action mới theo cooldown.

## SMTP và credential

SUPER_ADMIN có thể chọn corporate/private DNS/IPv4/IPv6 host hợp lệ, port1..65535. Chỉ PLATFORM_SMTP được cấu hình; bỏ notificationProviderId trong PUT để dùng mặc định. ID catalog SMTP cũ giữ nguyên để tương thích cấu hình/credential đã lưu; response dùng PLATFORM_SMTP. Demo không thể save/activate/test/send. CR/LF/control trong header hoặc rendered subject bị chặn. STARTTLS=require upgrade, SSL_TLS=TLS-on-connect; NONE là unencrypted, không nên dùng production. Certificate/hostname verification giữ nguyên; không protocol logger. Operation deadline30s, dispose/close session; safe failure categories thay raw provider exception.

Credential replacement AES-GCM với fresh nonce, bound config ID/key version; GET chỉ credentialConfigured. Omit/null/empty giữ credential; whitespace-only/mask bị từ chối. Decrypt ngay trước transport authentication, không cache/log plaintext; managed strings không đảm bảo wipe hoàn hảo. NONE không authentication; USER_PASSWORD/APP_PASSWORD dùng SMTP password hoặc App Password. OAUTH2 không được cấu hình trong SMTP global. Chọn NONE loại bỏ username/credential theo constraint hiện có.

POST /api/admin/email-configuration/test kiểm tra saved config, connect/TLS/auth/disconnect; không gửi email hoặc persist verification flag. INACTIVE config có thể test; ACTIVE không đồng nghĩa verified. Limit **10/account/minute/process**, independent buckets, no queue;429 RATE_LIMITED/Retry-After, không gọi transport khi vượt limit.

**Notification uses gRPC with IAM: NO.** Source/project/generated-package audit finds no gRPC packages, .proto, AddGrpc/MapGrpcService, GrpcChannel/CallInvoker or application/grpc configuration. Admin authority: HttpClient JSON GET `/api/accounts/me` and GET `/api/accounts/me/permissions?scopeType=PLATFORM`; inbound delivery: protected controller POST `/api/internal/email-deliveries`, hidden from Swagger. Both boundaries are REST/HTTP(S), not gRPC. HTTPS required outside Development by existing auth policy. IAM caller remains external; no IAM implementation, project reference or direct iam_db access.

## Chạy Development

Local Development: `https://localhost:5700`; Swagger UI: `https://localhost:5700/swagger/index.html`; JSON: `https://localhost:5700/swagger/v1/swagger.json`, chỉ Development.

Docker HTTPS opt-in: `deploy/docker-compose.notification-https.yml`, host `5700` → HTTPS `8081` (`5700:8081`); internal HTTP `8080` stays available at `http://notification-service:8080`. Base Compose without the override retains HTTP-only `5701:8080` when no external certificate is supplied; it is a fallback, not the canonical manual Swagger setup. No redirect added: local profile has only HTTPS, and conditional HttpsRedirection remains disabled for internal Docker traffic. Gateway local target is HTTPS localhost:5700; Docker override explicitly keeps HTTP notification-service:8080. No Gateway5000/IAM5100 port change.

Local prerequisite: `dotnet dev-certs https --check --trust` checks only; if needed, the developer runs `dotnet dev-certs https --trust` to install trust. This audit found an already trusted certificate and did not install trust/export a private key. Docker requires an externally supplied readable PFX and password: NOTIFICATION_HTTPS_CERT_PATH / NOTIFICATION_HTTPS_CERT_PASSWORD, represented in docs only as <NOTIFICATION_HTTPS_CERT_PATH> / <NOTIFICATION_HTTPS_CERT_PASSWORD>. Mount read-only at /https/notification.pfx, grant container app least-privilege read access; never put key/password in image, source, appsettings or report. **Docker HTTPS runtime: BLOCKED — DEVELOPMENT CERTIFICATE NOT SUPPLIED.** No TLS-validation bypass.

Container health probe http://localhost:8080/health; host probes use https://localhost:5700/health, /health/live, /health/ready. Public inventory10 paths/12 operations; health riêng /health, /health/live, /health/ready. Live không phụ thuộc DB/SMTP; readiness kiểm tra DB/migrations, không SMTP/key/IAM Internet.

Supply ngoài source qua environment, Development user-secrets (API ID BizConnect-Notification-LocalDevelopment) hoặc deployment secret store:

| Setting | Mục đích |
| --- | --- |
| ConnectionStrings__DefaultConnection | notification_db/notification_user; EF cần environment |
| CredentialEncryption__CurrentKeyVersion | Version ID1..50 ASCII letters/digits/_/- |
| CredentialEncryption__Keys__<version> | <NOTIFICATION_MASTER_KEY>, base64 random32-byte AES; giữ referenced old keys |
| IamIdentity__BaseUrl | Actual trusted IAM origin; HTTPS ngoài Development |
| InternalEmail__Credentials__<keyId> | <IAM_NOTIFICATION_SERVICE_CREDENTIAL>, independent random32..512 non-whitespace characters |

IAM cần matching NotificationDelivery__BaseUrl/KeyId/Credential và ActionLinks__PublicBaseUrl/VerifyEmailRoute/ResetPasswordRoute/AcceptStaffInvitationRoute. Frontend origin HTTPS, routes relative; chưa có actual route trong repo. Không ghi credential/master key vào appsettings, source, Markdown hoặc TRX; không tự generate key lúc startup.

Từ thư mục service, sau khi cấp external DB connection:

```powershell
dotnet restore BizConnect.Notification.sln
dotnet tool restore
dotnet build BizConnect.Notification.sln --no-restore
dotnet ef database update --project src/BizConnect.Notification.Infrastructure --startup-project src/BizConnect.Notification.Infrastructure --no-build
dotnet ef migrations has-pending-model-changes --project src/BizConnect.Notification.Infrastructure --startup-project src/BizConnect.Notification.Infrastructure --no-build
dotnet dev-certs https --check --trust
# If trust is missing, run dotnet dev-certs https --trust before launching.
dotnet run --project src/BizConnect.Notification.API --no-build --launch-profile https
```

Tests cần external NOTIFICATION_TEST_DB_CONNECTION, dùng notification_user và owned random schemas:

```powershell
dotnet test BizConnect.Notification.sln --no-build --logger trx --results-directory ../../.artifacts/notification-https-grpc-audit/final-tests
```

Fresh HTTPS + IAM protocol audit: **25/25 passed** (8 Unit/7 Infrastructure/10 API),0 failed/skipped; build0 errors/0 warnings; EF clean. Không chạy IAM suite; harness phụ thuộc IAM implementation đã gỡ. Notification-side contracts vẫn được kiểm chứng trong 25 tests. Chi tiết được ghi ở [master testing source](docs/testing/NOTIFICATION-TEST-REPORT-SOURCE.md#6-current-authoritative-result); không dùng số cũ làm evidence mới. [Swagger checklist](docs/NOTIFICATION-SWAGGER-TEST-GUIDE.md), [runbook](docs/NOTIFICATION-SWAGGER-RUNBOOK.md), [FE contract](docs/NOTIFICATION-FE-INTEGRATION.md) là ba hướng dẫn thực hành còn lại; đúng năm canonical files, không report theo phase riêng.

## Deployment limitations

External SMTP blocked vì chưa có credential; mailbox receipt và browser routes chưa verified. Rate limit per-process; SMTP crash không exactly-once. Ingress/APM ngoài repo phải exclude confidential bodies và redact Authorization/X-IAM-Delivery-Credential; production-scale load chưa kiểm chứng. Không background retry/schedule worker, broker/push, Tenant/Company SMTP hoặc Business Staff flow trong email core.
