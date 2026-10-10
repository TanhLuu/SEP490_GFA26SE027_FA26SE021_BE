# Notification FE integration — final contract

Current cross-service deployment/configuration, template-code and action URL contract: [IAM→Notification runbook](../../../docs/IAM-NOTIFICATION-EMAIL-INTEGRATION.md). The IAM adapter is implemented independently; private delivery remains excluded from the FE surface. Reference invitation version 2 avoids the legacy Association-name dependency; activate it explicitly without replacing historical content.

SUPER_ADMIN Web should provide an Email Configuration page and an Email Template Management page using these backend contracts; backend does not implement FE pages. AA, BO and CUSTOM staff have no access to either Platform administration surface. No Tenant/Company SMTP settings exist.

Direct API/Swagger: `https://localhost:5700`; existing gateway prefix: `http://localhost:5001/notification` (local target HTTPS5700, Docker downstream HTTP8080; gateway runtime not verified). Development Swagger is enabled; Optional Docker HTTPS host5700 → container8081 when external certificate supplied; internal HTTP http://notification-service:8080 is for containers only, never the browser. Base HTTP-only Docker fallback remains available; direct canonical Swagger/FE diagnostic URL is HTTPS5700. Deployment controls external origin/TLS.

**Runtime IAM-backed identity adapter IMPLEMENTED.** Browser sends only its legitimate IAM Bearer access JWT. Notification resolves account and current PLATFORM effective authority through IAM on every operation, with no role-claim inference/cache. Require SYSTEM SUPER_ADMIN; AA/BO/CUSTOM/no role403, invalid/revoked identity401. Missing external IamIdentity__BaseUrl denies401; upstream unavailable/timeout/malformed data503 IAM_IDENTITY_UNAVAILABLE. FE must never send role, X-Role or isSuperAdmin for authority; on503 keep the operation denied and show a retryable dependency error. Backend operator must configure IAM URL/certificate trust. Tests use controlled IAM HTTP responses, not a production mailbox/browser UAT.

## Email Configuration page

Base `/api/admin/email-configuration`:

| Method / suffix | Request | Success |
| --- | --- | --- |
| GET base | none | 200 `{configured,configuration}`; absent is false/null |
| GET /providers | none | 200 exactly one PLATFORM_SMTP option, including status |
| PUT base | form below | 200 safe configuration view |
| POST /activate | `{version}` | 200 ACTIVE/default; enables global PLATFORM_SMTP metadata |
| POST /deactivate | `{version}` | 200 INACTIVE, credential retained |
| POST /test | none | 200 configuration validation + connection/TLS/auth result; no application email sent |

Exact PUT fields:

| Field | UI contract |
| --- | --- |
| notificationProviderId | optional Guid/null; defaults to PLATFORM_SMTP; original SMTP ID remains compatible |
| version | null on initial create; latest long integer on update |
| smtpHost | required DNS/IPv4/IPv6 host, ≤255; no scheme/path/CR/LF |
| smtpPort | integer1..65535; no hardcoded server default |
| securityMode | NONE / SSL_TLS / STARTTLS |
| authType | NONE / USER_PASSWORD / APP_PASSWORD (SMTP/App Password); OAUTH2 rejected |
| username | nullable ≤320; required for non-NONE auth |
| credential | optional replacement; omit/null/empty preserves; replacement1..4096, never trim |
| fromEmail | required valid email ≤320 |
| fromDisplayName | required1..150; no header controls |
| replyToEmail | null or valid email ≤320 |

Use string enum values, not integers. Metadata is trimmed; CR/LF/control input is rejected before normalization. Auth NONE clears username/credential to satisfy the existing persistence constraint. First USER_PASSWORD/APP_PASSWORD save requires username and a credential.

GET's configuration and write responses contain: emailConfigurationId, notificationProviderId, providerCode, smtpHost, smtpPort, securityMode, authType, username, credentialConfigured, fromEmail, fromDisplayName, replyToEmail, status, isDefault, version, createdByAccountId, updatedByAccountId, createdAt, updatedAt. No password/ciphertext/key version is returned. Account IDs are output audit data, not editable authority fields.

Credential UX: show an empty replacement input and `Credential configured: Yes/No`. Leave untouched →omit the field or send null/empty. Typing a new secret →send that value once. Clearing the UI input →omit/null/`""`; saved credential is preserved. Never preload `********`, bullets or a retrieved password; mask-only input is invalid. Avoid logging the request or storing credentials in browser persistence/telemetry.

Version starts0; successful writes and status changes increment it. Always use the returned value. On409 reload current data, show the conflict and let the administrator review/reapply; never auto-overwrite. An unchanged save may still increment version.

Configuration status INACTIVE/ACTIVE is separate from SMTP verification. `/test` validates the current saved configuration, connects/TLS/authenticates and disconnects without an application email or persisted verification flag. INACTIVE configurations may be tested. Activation checks structure/enables metadata only; deactivation preserves the secret/history.

Display configuration validation as Valid/Invalid. Initially show connection Not tested; reset that display on a configuration edit. Map the response as follows:

| status | UI connection state |
| --- | --- |
| SMTP_VERIFIED, connectionVerified=true | Verified |
| SMTP_AUTHENTICATION_FAILED | Authentication failed |
| SMTP_CONNECTION_FAILED | Connection failed |
| SMTP_TLS_FAILED | TLS failed |
| SMTP_TIMEOUT | Timeout |
| CONFIGURATION_INVALID, configurationValid=false | Not tested; show safe errors[] codes |
| SMTP_CREDENTIAL_INVALID / CREDENTIAL_ENCRYPTION_UNAVAILABLE | Credential/key unavailable; operator action |
| SMTP_PROVIDER_ERROR / SMTP_CANCELLED | Verification failed / cancelled |

Success body: `{configurationValid:true,connectionVerified:true,status:"SMTP_VERIFIED",errors:[]}`. Transport failure returns200 with configurationValid=true, connectionVerified=false and the stable code in status/errors. No configuration returns CONFIGURATION_INVALID / EMAIL_CONFIGURATION_NOT_FOUND. Never display raw provider exceptions or credential data. A controlled automated SMTP_VERIFIED result is not proof of real SMTP reachability; manual FE/admin access requires external IAM URL configuration and legitimate current IAM authority.

## Email Template Management page

Base `/api/admin/email-templates`:

| Method / suffix | Request | Success |
| --- | --- | --- |
| GET base | none | 200 array |
| GET /{templateId} | none | 200 detail |
| GET /{templateId}/versions | none | 200 EMAIL history |
| POST /{templateId}/versions | `{subjectTemplate,bodyTemplate}` | 201 new inactive version |
| POST /{templateId}/versions/{versionId}/activate | `{expectedActiveVersionId}` | 200 active version; null only when no active system version |

Template detail: notificationTemplateId, code, name, status, allowedPlaceholders, requiredPlaceholders, versions. Version fields: templateVersionId, versionNo, channel, subjectTemplate, bodyTemplate, isActive, createdAt, activatedAt. List shows code/name/status and active system email version; detail shows history, content and variable policy. Only EMAIL versions are exposed; the Development IN_APP record remains in the database.

Editing creates a new version; there is no in-place edit/delete, draft editor, template create/deactivate or full rendering API. The API allocates N+1 per template/EMAIL; never calculate/submit the number. The database and activation enforce one active EMAIL version per template. Activation compares expectedActiveVersionId; concurrent stale changes return409. Keep historical versions visible and read-only, including first activatedAt.

Subject required1..300 with no controls; body required1..100000; one bodyTemplate field holds content, not separate HTML/text fields. Templates and delivery have no locale field. All versions remain visible/read-only and may be explicitly activated. Placeholder identity remains case-sensitive.

Variables use exact case-sensitive {{variable}} syntax. Verification/reset allow displayName/actionUrl/expiresAt and require actionUrl/expiresAt. Invitation also allows inviterDisplayName/roleName and legacy associationName; only actionUrl/expiresAt are catalog-required. Every placeholder actually used by a version must still be supplied. IAM owns inviter/role metadata but not Association names: create a new adapted DB version instead of inventing associationName or overwriting history. DEMO_NOTICE allows displayName. Prefer returned variable catalog over UI duplication. Renderer uses encoded replacement, no scripting; passive HTML and HTTPS URL rules remain. FE displays content as inert text; no public send contract exists.

```json
{
  "subjectTemplate": "Thông báo bảo mật",
  "bodyTemplate": "Xin chào {{displayName}}, mở {{actionUrl}} trước {{expiresAt}}."
}
```

## Errors and operational status

ProblemDetails: status/title/code with optional traceId; no custom correlationId or field-error/pagination convention. Invalid request JSON/enums/model binding →400 INVALID_REQUEST without echoing submitted values.

| HTTP | Codes / UI action |
| --- | --- |
| 400 | EMAIL_CONFIGURATION_INVALID, EMAIL_CREDENTIAL_REQUIRED, EMAIL_PROVIDER_INVALID, EMAIL_TEMPLATE_INVALID, TEMPLATE_PLACEHOLDER_INVALID; correct input |
| 401 | UNAUTHENTICATED; trusted identity unavailable/invalid |
| 403 | FORBIDDEN; no Platform admin authority |
| 404 | EMAIL_CONFIGURATION_NOT_FOUND, EMAIL_TEMPLATE_NOT_FOUND, EMAIL_TEMPLATE_VERSION_NOT_FOUND, NOT_FOUND |
| 409 | CONCURRENCY_CONFLICT; reload and review |
| 429 | RATE_LIMITED on /test; disable retry until Retry-After |
| 503 | IAM_IDENTITY_UNAVAILABLE: deny operation, allow retry; CREDENTIAL_ENCRYPTION_UNAVAILABLE: operator must supply external key, never ask FE to upload a master key |
| 500 | INTERNAL_ERROR; use traceId for support, no raw exception expected |

Anonymous health/live remain200 without DB/SMTP; readiness200/503 verifies persistence only. SystemInfo reports phase=DeliveryCore, emailDelivery=SMTP_TRANSPORT_IMPLEMENTED, externalSmtpVerification=NOT_VERIFIED. External Internet SMTP is NOT VERIFIED. Notification internal delivery/service authentication and IAM-backed identity lookup are IMPLEMENTED. IAM caller/sender adapter is implemented separately in IAM Infrastructure; see the current email integration runbook. Controlled Notification tests use IAM HTTP responses and producer requests, not IAM implementation or iam_db. A separate local cross-service harness verified real MailKit loopback SMTP acceptance; external mailbox NOT VERIFIED. Web verification/reset routes exist; invitation needs the dedicated recipient-route fix. External SMTP requires operator credentials. Broker/push/retry/scheduling workers remain NOT IMPLEMENTED. Notification owns templates/providers/transport/attempts and encrypted SMTP storage; IAM retains verification/invitation/action-token lifecycle and reset authority. No public/free-form delivery endpoint was added. Raw action URL/token/rendered security content/recipient address is not persisted; SENT means SMTP accepted, not inbox delivery.

## Loading, rate limit và confidential actions

GET config/providers/templates có loading/error/empty states riêng; disable save/activate khi mutation pending. PUT/create/activate xong dùng returned version và refetch detail/history.409 reload và yêu cầu admin review, không auto-merge credential.503 IAM_IDENTITY_UNAVAILABLE là lỗi dependency tạm thời; giữ operation denied và cho retry, không hiển thị thành thiếu quyền nếu HTTP không403.

/test:10 calls/account/minute/process, buckets independent;429 RATE_LIMITED với Retry-After, disable Test đến hết thời gian. Request không queue/SMTP khi rejected. Connectivity state ban đầu NOT_TESTED; SMTP_VERIFIED là connected/authenticated, không receipt. ACTIVE là eligibility riêng và không persist verification flag; reset connectivity UI sau config edit. NONE unencrypted, không dùng production; corporate/private valid hosts được SUPER_ADMIN chọn, không ordinary client override.

Internal POST /api/internal/email-deliveries không phải FE surface và ẩn khỏi Swagger. IAM caller adapter nằm trong IAM Infrastructure của monorepo; dedicated service keys và action URLs do operator cấp ngoài source, browser không gửi service credential. No public relay; no Account/reset/invitation authority chuyển sang Notification.

External SMTP/mailbox NOT VERIFIED; required credentials are operator configuration. Web verify/reset pages and the separate invitation recipient fix consume the configured action contract: đọc token, submit đúng IAM POST body, remove sensitive URL bằng history.replaceState khi có thể; không analytics, browser persistence hoặc log token/full URL. Ingress/APM ngoài repo phải exclude confidential bodies và redact Authorization/service headers; production-scale load chưa verified.


**Notification uses gRPC with IAM: NO.** Source/project/generated-package audit finds no gRPC packages, .proto, AddGrpc/MapGrpcService, GrpcChannel/CallInvoker or application/grpc configuration. Admin authority: HttpClient JSON GET `/api/accounts/me` and GET `/api/accounts/me/permissions?scopeType=PLATFORM`; inbound delivery: protected controller POST `/api/internal/email-deliveries`, hidden from Swagger. Both boundaries are REST/HTTP(S), not gRPC. HTTPS required outside Development by existing auth policy. IAM caller is a separate IAM Infrastructure HTTP adapter; Notification has no IAM project reference or direct iam_db access.

Local prerequisite: `dotnet dev-certs https --check --trust` checks only; if needed, the developer runs `dotnet dev-certs https --trust` to install trust. This audit found an already trusted certificate and did not install trust/export a private key. Docker requires an externally supplied readable PFX and password: NOTIFICATION_HTTPS_CERT_PATH / NOTIFICATION_HTTPS_CERT_PASSWORD, represented in docs only as <NOTIFICATION_HTTPS_CERT_PATH> / <NOTIFICATION_HTTPS_CERT_PASSWORD>. Mount read-only at /https/notification.pfx, grant container app least-privilege read access; never put key/password in image, source, appsettings or report. **Docker HTTPS runtime: BLOCKED — DEVELOPMENT CERTIFICATE NOT SUPPLIED.** No TLS-validation bypass.

## Locale removal migration

Migration `20261010070745_RemoveTemplateLocale` removes `notification_template_version.locale`, its checks and the locale component of both unique indexes. The immutable-history trigger is updated. IDs, version numbers, content, activation state/timestamps and delivery records are preserved. No language default/configuration is needed.

The migration fails before changing schema if existing translations would collide by template/channel/version number or if multiple versions are active for one template/channel; an operator must reconcile that data explicitly. Down restores a valid vi-VN metadata column but cannot recover languages deleted by Up. Keep a metadata backup if rollback language fidelity matters.

REST producers no longer send locale. gRPC field 3 and the name locale are reserved and must never be reused. Restart/deploy Notification, IAM and Company together so old REST clients do not continue sending retired fields. Service trust, template whitelist, SMTP encryption, correlation and idempotency are unchanged.
