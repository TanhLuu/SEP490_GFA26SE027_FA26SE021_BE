# Notification Swagger test guide

Final checklist,03-10-2026. Automated evidence is in master source; these manual steps are not human UAT. Development: `https://localhost:5700/swagger/index.html`; JSON: `/swagger/v1/swagger.json`. Check/trust normal ASP.NET Development certificate, then start `--launch-profile https` as in the runbook. HTTPS UI/JSON and three health routes returned200 with normal certificate validation; fresh inventory10 paths/12 operations. Production SMTP/Notification-side adapters exist; IAM sender is an external dependency. **External SMTP BLOCKED — CREDENTIAL NOT SUPPLIED**. Public Swagger remains10 paths/12 operations; the authenticated internal delivery endpoint is hidden. Controlled Notification HTTP-contract tests pass; browser click requires configured frontend routes.

## Authorization boundary

Every `/api/admin/*` operation requires a trusted authenticated SYSTEM `SUPER_ADMIN` at PLATFORM scope with a valid Account ID. Anonymous →401 `UNAUTHENTICATED`; verified AA/BO/CUSTOM or wrong scope →403 `FORBIDDEN`.

**Runtime IAM-backed identity adapter IMPLEMENTED.** Configure IamIdentity__BaseUrl externally, e.g. the actual IDE IAM HTTPS5100 origin or Development Docker http://iam-service:8080. Use normal certificate trust; never accept-all certificates. Swagger Authorize uses a legitimate IAM access JWT; Notification calls account/profile and PLATFORM effective-permission endpoints for live authority. SUPER_ADMIN SYSTEM allowed; AA/BO/CUSTOM/no role403; revoked/invalid401; IAM dependency/timeout/malformed503 IAM_IDENTITY_UNAVAILABLE. Missing base URL denies401. No X-Role/test-header/development bypass. Controlled IAM HTTP tests verify the real adapter contract; manual browser integration still needs deployment configuration.

Workflows below are verified by PostgreSQL API tests. Manual operation requires configured IAM connectivity and a current legitimate PLATFORM SUPER_ADMIN JWT. Notification internal delivery/service authentication and IAM-backed identity lookup are IMPLEMENTED. IAM caller/sender adapter is implemented in the completed IAM–Notification integration; see [runbook](../../../docs/IAM-NOTIFICATION-EMAIL-INTEGRATION.md). Controlled Notification tests use IAM HTTP responses and producer requests, not IAM implementation or iam_db. External mailbox NOT VERIFIED. Web invitation action is provided by separate commit 923b519; local loopback SMTP acceptance is verified. Production SMTP still requires operator configuration/credentials.

## Email configuration

Base: `/api/admin/email-configuration`. All successful operations return200.

| Operation | Exact input | Expected / negative checks |
| --- | --- | --- |
| GET base | none | `{configured:false,configuration:null}` if absent; otherwise safe configuration DTO |
| GET /providers | none | EMAIL metadata array: notificationProviderId, providerCode, name, status |
| PUT base | JSON below | Create with version=null; update with latest version; create INACTIVE; stale/missing update version →409 |
| POST /activate | `{ "version": <current> }` | ACTIVE/default; enables selected EMAIL provider metadata; no SMTP connection |
| POST /deactivate | `{ "version": <current> }` | INACTIVE/not-default; row and credential preserved |
| POST /test | no body | Validate saved configuration; connect/TLS/auth through transport; disconnect without application email or mutation |

```json
{
  "notificationProviderId": "<PROVIDER_ID>",
  "version": null,
  "smtpHost": "mail.example.test",
  "smtpPort": 2525,
  "securityMode": "STARTTLS",
  "authType": "USER_PASSWORD",
  "username": "mailer@example.test",
  "credential": "<SMTP_CREDENTIAL>",
  "fromEmail": "mailer@example.test",
  "fromDisplayName": "BizConnect",
  "replyToEmail": null
}
```

Enums: securityMode=`NONE|SSL_TLS|STARTTLS`; authType=`NONE|USER_PASSWORD|APP_PASSWORD|OAUTH2`. Strings only; undefined/numeric enum input rejected. STARTTLS requires upgrade; SSL_TLS uses implicit TLS; NONE is unencrypted. No certificate/hostname bypass. USER_PASSWORD/APP_PASSWORD authenticate with the encrypted saved credential; OAUTH2 uses XOAUTH2 with the supplied access credential, without acquisition/refresh.

Host ≤255 (DNS/IPv4/IPv6 form), port1..65535, sender email ≤320, display name1..150, optional Reply-To email ≤320, optional username ≤320. Metadata CR/LF/control characters are rejected before trimming. Non-NONE authentication requires username and existing/replacement credential. NONE requires both absent. No credential-removal API exists; switching to NONE cannot silently erase an existing secret.

Credential omitted/null →preserve. Nonblank replacement1..4096 characters →encrypt without trimming. Empty/whitespace/mask-only input →400. No read DTO returns plaintext/ciphertext/key version/master key; only `credentialConfigured`. Missing/malformed external key during replacement →503 and no save. Preservation does not decrypt the existing secret.

GET wraps the view in `configuration`; PUT/activate/deactivate return it directly. Fields: emailConfigurationId, notificationProviderId, providerCode, smtpHost, smtpPort, securityMode, authType, username, credentialConfigured, fromEmail, fromDisplayName, replyToEmail, status, isDefault, version, createdByAccountId, updatedByAccountId, createdAt, updatedAt. Version starts0 and increments on every update/status change. Actor IDs come from verified identity, not the request.

```json
{
  "configurationValid": true,
  "connectionVerified": true,
  "status": "SMTP_VERIFIED",
  "errors": []
}
```

Test without configuration →200, configurationValid=false, connectionVerified=false, status=CONFIGURATION_INVALID, errors=[EMAIL_CONFIGURATION_NOT_FOUND]. Invalid saved configuration also returns CONFIGURATION_INVALID with closed validation codes. An INACTIVE saved configuration may be tested; delivery requires ACTIVE configuration/provider. ACTIVE does not mean SMTP verified. Deactivation retains credential/provider metadata but blocks delivery.

| /test status | configurationValid / connectionVerified | Meaning |
| --- | --- | --- |
| SMTP_VERIFIED | true / true | Connection, required TLS and configured authentication succeeded; no email sent |
| SMTP_AUTHENTICATION_FAILED | true / false | Authentication rejected |
| SMTP_CONNECTION_FAILED | true / false | DNS/socket/connection failure |
| SMTP_TLS_FAILED | true / false | TLS handshake or required TLS unavailable |
| SMTP_TIMEOUT | true / false | Operation deadline reached |
| SMTP_CREDENTIAL_INVALID | true / false | Missing/corrupt encrypted credential |
| CREDENTIAL_ENCRYPTION_UNAVAILABLE | true / false | External referenced key unavailable |
| SMTP_PROVIDER_ERROR / SMTP_CANCELLED | true / false | Sanitized provider failure / cancellation |
| CONFIGURATION_INVALID | false / false | Validation failure; transport not called |

Failure errors[] contains stable codes, never provider exception text or secrets. No verification flag is persisted. Normal tests use controlled transport; SMTP_VERIFIED is **not evidence of real provider reachability**. Manual calls require externally configured IAM URL and a legitimate current SUPER_ADMIN JWT.

## Email templates

Base: `/api/admin/email-templates`; IDs are Guid values from GET results.

| Operation | Exact input | Expected |
| --- | --- | --- |
| GET base | none | 200 array of templates with EMAIL versions; four seeded templates |
| GET /{templateId} | none | 200 template with allowedPlaceholders, requiredPlaceholders, versions |
| GET /{templateId}/versions | none | 200 EMAIL history ordered descending versionNo |
| POST /{templateId}/versions | subjectTemplate, bodyTemplate | 201 new inactive version, atomic next number per template/EMAIL |
| POST /{templateId}/versions/{versionId}/activate | `{ "expectedActiveVersionId": null }` initially; later current active ID | 200 switches one active EMAIL version per template; stale active ID →409 |

```json
{
  "subjectTemplate": "Thông báo bảo mật",
  "bodyTemplate": "Xin chào {{displayName}}, mở {{actionUrl}} trước {{expiresAt}}."
}
```

Actual codes: `EMAIL_VERIFICATION_EMAIL`, `PASSWORD_RESET_EMAIL`, `ASSOCIATION_STAFF_INVITATION_EMAIL`, `DEMO_NOTICE`. Persisted codes map to the approved logical IAM contract EMAIL_VERIFICATION, PASSWORD_RESET and ASSOCIATION_STAFF_INVITATION; DEMO_NOTICE is not a delivery input. No template create/delete/deactivate or historical-content update API exists.

Subject1..300 characters, no controls/header injection; body1..100000; no locale field exists in template or delivery contracts. Channel is fixed EMAIL. There is one `bodyTemplate`, no separate HTML/text fields or render/send operation.

| Code | Exact allowed variables | Required |
| --- | --- | --- |
| EMAIL_VERIFICATION_EMAIL / PASSWORD_RESET_EMAIL | displayName, actionUrl, expiresAt | actionUrl, expiresAt |
| ASSOCIATION_STAFF_INVITATION_EMAIL | displayName, actionUrl, expiresAt, inviterDisplayName, roleName, associationName (legacy) | actionUrl, expiresAt |
| DEMO_NOTICE | displayName | none |

Syntax exactly `{{variable}}`, case-sensitive. Unknown/executable/malformed placeholders or unmatched braces →400. No scripting/reflection/eval. Passive HTML only: scripts/active elements/event attributes/unsafe URI schemes are rejected. An attribute placeholder is allowed only as an entire quoted anchor href containing {{actionUrl}}; no actionUrl in subject. Delivery HTML-encodes every replacement, validates an absolute HTTPS actionUrl without userinfo/control characters, rejects duplicate/null/unknown/missing values and bounds lengths. A variable used by the selected version must be provided even if optional in its catalog. Template selection uses the logical code and its single active EMAIL version, with no language input. Seeded/new versions remain inactive until explicit activation; switching preserves history/first activatedAt. Reseed preserves admin edits.

TemplateView fields: notificationTemplateId, code, name, status, allowedPlaceholders, requiredPlaceholders, versions. Version: templateVersionId, versionNo, channel, subjectTemplate, bodyTemplate, isActive, createdAt, activatedAt.

## Errors and operational checks

ProblemDetails includes status/title/code and optional traceId; never credential/database error/stack trace. Invalid JSON/model binding →400 `INVALID_REQUEST`.

| HTTP | Actual codes |
| --- | --- |
| 400 | EMAIL_CONFIGURATION_INVALID, EMAIL_CREDENTIAL_REQUIRED, EMAIL_PROVIDER_INVALID, EMAIL_TEMPLATE_INVALID, TEMPLATE_PLACEHOLDER_INVALID |
| 401 / 403 | UNAUTHENTICATED / FORBIDDEN |
| 404 | EMAIL_CONFIGURATION_NOT_FOUND, EMAIL_TEMPLATE_NOT_FOUND, EMAIL_TEMPLATE_VERSION_NOT_FOUND; unknown route NOT_FOUND |
| 409 | CONCURRENCY_CONFLICT |
| 429 | RATE_LIMITED; /test only, honor Retry-After |
| 503 | IAM_IDENTITY_UNAVAILABLE, CREDENTIAL_ENCRYPTION_UNAVAILABLE |
| 500 | INTERNAL_ERROR |

Anonymous GET `/health`, `/health/live` →200 without DB/SMTP; `/health/ready` →200 with DB/migrations or503. `/api/system/info` →200, phase=DeliveryCore, emailDelivery=SMTP_TRANSPORT_IMPLEMENTED, externalSmtpVerification=NOT_VERIFIED. Development Swagger UI/JSON →200 at localhost:5700; optional Docker HTTPS5700:8081 with external certificate; internal HTTP http://notification-service:8080; other environments →404. OpenAPI:10 paths/12 operations, excluding health routes.

Database:13 business tables,3 migrations,8 internal FKs,53 CHECKs. The third migration permits null Account ID only for the pre-account invitation application contract and adds a unique null-recipient index; no table/raw-secret storage is added. Public seed4/4/5/2 remains unconfigured. POST /api/internal/email-deliveries requires separate external IAM service credentials and is hidden from normal Swagger; public count remains10 paths/12 operations. It accepts only logical template/recipient/variables/IDs, rejects unknown fields and arbitrary SMTP/subject/body. User JWT or service-name header alone cannot authorize it. Token/URL/rendered content remains transient; endpoint controlled tests pass. Notification internal delivery/service authentication and IAM-backed identity lookup are IMPLEMENTED. IAM caller/sender adapter is implemented in the completed IAM–Notification integration; see [runbook](../../../docs/IAM-NOTIFICATION-EMAIL-INTEGRATION.md). Controlled Notification tests use IAM HTTP responses and producer requests, not IAM implementation or iam_db. External mailbox NOT VERIFIED. Web invitation action is provided by separate commit 923b519; local loopback SMTP acceptance is verified. Production SMTP still requires operator configuration/credentials. No Business Staff/Tenant/Company SMTP or durable token retry.

## Public/system checklist và common negatives

Các bảng config/template phía trên bao phủ11 admin operations: tất cả cần IAM Bearer, SYSTEM SUPER_ADMIN @ PLATFORM; không query/pagination/body role. Base path + suffix là exact route. Body/version cho mỗi mutation được ghi trong bảng; reads không version.404 dùng valid Guid không tồn tại; malformed Guid path không match route nên404. Unknown JSON fields bị reject ở internal contract; admin model-binding invalid JSON/enums trả INVALID_REQUEST, không echo values.

| Method/path | Purpose/actor/input | Success | Important negatives / secret safety |
| --- | --- | --- | --- |
| GET /api/system/info | Anonymous, no input; service status | 200 service=Notification,status=Running,emailDelivery=SMTP_TRANSPORT_IMPLEMENTED,externalSmtpVerification=NOT_VERIFIED,phase=DeliveryCore | Không config/credential; unknown route404 NOT_FOUND; không version |
| GET /health, /health/live | Anonymous, no input; liveness | 200 independent of DB/SMTP | Không SMTP connection, no credential; health nằm ngoài Swagger |
| GET /health/ready | Anonymous, no input; DB/migrations | 200 healthy /503 unavailable schema/DB | SMTP/key absence không tự làm readiness fail; health ngoài Swagger |

Common tests trên mọi admin operation: no bearer/invalid/revoked identity401; verified AA/BO/CUSTOM/no-role403; spoof X-Role/isSuperAdmin không có authority. IAM unavailable/timeout/malformed503 IAM_IDENTITY_UNAVAILABLE. Missing IamIdentity__BaseUrl401. Expected errors/projections không có token/password/ciphertext/master key/upstream stack; unexpected500 INTERNAL_ERROR cũng là safe ProblemDetails, không cố làm hỏng public DB để thử.

Config negatives: invalid host/port/CRLF/enum/email400 EMAIL_CONFIGURATION_INVALID; required credential gap400 EMAIL_CREDENTIAL_REQUIRED; wrong-channel/nonexistent provider400 EMAIL_PROVIDER_INVALID; stale/missing mutation version409 CONCURRENCY_CONFLICT. Activate absent404 EMAIL_CONFIGURATION_NOT_FOUND. Credential omission/null preserve; empty gi? credential; mask400. Explicit activation enables selected provider; merely creating config does not.

Template negatives: absent valid template/version Guid404 EMAIL_TEMPLATE_NOT_FOUND/EMAIL_TEMPLATE_VERSION_NOT_FOUND; bad subject/body/context400 EMAIL_TEMPLATE_INVALID; unknown/malformed/required placeholders400 TEMPLATE_PLACEHOLDER_INVALID; stale expectedActiveVersionId409 CONCURRENCY_CONFLICT. Historical active content immutable; no edit/delete endpoint. Success POST version201 (not200).

/test negatives: after10 calls/account/minute/process,429 RATE_LIMITED + Retry-After, transport not called; another verified account has its own bucket. Missing/invalid config200 CONFIGURATION_INVALID; transport safe statuses remain200 and false. Rate limit per-process, not distributed. No application email, no persisted connection flag. Real Internet /test **BLOCKED — CREDENTIAL NOT SUPPLIED**, not a fake SMTP_VERIFIED result. Actual mailbox receipt và browser click chưa verified.

Source TLS uses required STARTTLS/SSL_TLS, no accept-any validation; NONE unencrypted, not for production. Header validation/encoding/idempotency/rotation/host restart are automated-controlled evidence, not a manually completed Swagger checklist. Raw action URL/token/rendered content remains transient; no durable retry. Deployment ingress/APM must exclude body capture and redact sensitive headers.


**Notification uses gRPC with IAM: NO.** Source/project/generated-package audit finds no gRPC packages, .proto, AddGrpc/MapGrpcService, GrpcChannel/CallInvoker or application/grpc configuration. Admin authority: HttpClient JSON GET `/api/accounts/me` and GET `/api/accounts/me/permissions?scopeType=PLATFORM`; inbound delivery: protected controller POST `/api/internal/email-deliveries`, hidden from Swagger. Both boundaries are REST/HTTP(S), not gRPC. HTTPS required outside Development by existing auth policy. IAM caller remains external; no IAM implementation, project reference or direct iam_db access.

Docker HTTPS opt-in: `deploy/docker-compose.notification-https.yml`, host `5700` → HTTPS `8081` (`5700:8081`); internal HTTP `8080` stays available at `http://notification-service:8080`. Base Compose without the override retains HTTP-only `5701:8080` when no external certificate is supplied; it is a fallback, not the canonical manual Swagger setup. No redirect added: local profile has only HTTPS, and conditional HttpsRedirection remains disabled for internal Docker traffic. Gateway local target is HTTPS localhost:5700; Docker override explicitly keeps HTTP notification-service:8080. No Gateway5000/IAM5100 port change.

Local prerequisite: `dotnet dev-certs https --check --trust` checks only; if needed, the developer runs `dotnet dev-certs https --trust` to install trust. This audit found an already trusted certificate and did not install trust/export a private key. Docker requires an externally supplied readable PFX and password: NOTIFICATION_HTTPS_CERT_PATH / NOTIFICATION_HTTPS_CERT_PASSWORD, represented in docs only as <NOTIFICATION_HTTPS_CERT_PATH> / <NOTIFICATION_HTTPS_CERT_PASSWORD>. Mount read-only at /https/notification.pfx, grant container app least-privilege read access; never put key/password in image, source, appsettings or report. **Docker HTTPS runtime: BLOCKED — DEVELOPMENT CERTIFICATE NOT SUPPLIED.** No TLS-validation bypass.
