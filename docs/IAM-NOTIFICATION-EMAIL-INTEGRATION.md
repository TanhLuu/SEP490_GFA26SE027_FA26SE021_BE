# IAM → Notification email integration

Current scope: verification/register/resend, forgot/reset password, staff invitation/resend. IAM owns account/invitation state and legitimate single-use tokens; Notification owns active templates, encrypted SMTP configuration, rendering and durable delivery attempts. Controllers retain MediatR commands/queries. No cross-service project reference or database access is required.

## Operator configuration

IAM external configuration:

| Key | Value/constraint |
| --- | --- |
| `NotificationEmail__Enabled` | `true` to enable the real adapter; default `false` logs NOT_CONFIGURED |
| `NotificationEmail__BaseUrl` | Private Notification HTTPS origin, root path; never Gateway URL |
| `NotificationEmail__KeyId` | Producer key ID, ASCII letters/digits/underscore/hyphen, 1–50 |
| `NotificationEmail__Credential` | External secret, 32–512 characters, no whitespace |
| `NotificationEmail__WebBaseUrl` | Canonical Web HTTPS origin, root path, no credentials/query/fragment |
| `NotificationEmail__Locale` | Exact active template locale; default `vi-VN`, no implicit fallback |
| `NotificationEmail__AllowDevelopmentHttp` | Default false; HTTP only in Development when explicitly enabled; browser origin must be loopback |

Notification external configuration:

| Key | Value/constraint |
| --- | --- |
| `InternalEmail__Credentials__<KeyId>` | Same producer secret; multiple IDs permit rotation, removal revokes next request |
| `CredentialEncryption__CurrentKeyVersion` | Operator-managed current encryption key version |
| `CredentialEncryption__Keys__<version>` | External base64 32-byte AES key; retain old versions while existing credentials use them |
| `ReferenceSeed__Enabled` | Creates missing reference catalog/versions only; never changes active selection or administrator history |
| `InternalEmail__AllowDevelopmentLoopbackActionUrls` | Default false; explicit Development-only allowance for loopback HTTP email targets |
| `ConnectionStrings__DefaultConnection` | Each service uses its own database/user; never share connection configuration |

HTTPS is required outside Development at both adapter configuration and private caller authentication. Provision certificates/trusted private-service addresses normally; there is no certificate-validation bypass. All key/password values belong in environment/secret storage, never source/frontend. SMTP host/security/auth/from/reply-to and encrypted replacement credential remain runtime SUPER_ADMIN administration. `/test` connects/TLS/authenticates; it neither sends a test email nor proves mailbox receipt. Null/omitted replacement credential preserves the saved secret. Save/status writes use the current version; stale writes return 409.

Before enabling delivery, save and activate SMTP configuration, then explicitly activate the intended EMAIL version for each exact locale. Templates are immutable after activation; create a new version and activate using `expectedActiveVersionId`, never overwrite history. No automatic active-version change happens during seeding/restart.

## Template and action contract

| IAM operation | Logical request code | Persisted template | Web path/query |
| --- | --- | --- | --- |
| Register / resend verification | `EMAIL_VERIFICATION` | `EMAIL_VERIFICATION_EMAIL` | `/verify-email?token=…` |
| Forgot password | `PASSWORD_RESET` | `PASSWORD_RESET_EMAIL` | `/reset-password?token=…` |
| Create / resend staff invitation | `ASSOCIATION_STAFF_INVITATION` | `ASSOCIATION_STAFF_INVITATION_EMAIL` | `/accept-invitation?token=…` |

Adapter URL-encodes the raw token exactly once; Web parses `token`, retains it in component memory and removes the query from the URL/history. Verification/reset submit anonymous IAM POST bodies `{token}` / `{token,newPassword}` via Gateway. Invitation inspect is anonymous POST `/iam/api/access-invitations/inspect`; an existing signed-in recipient submits `{token}` to `/accept`; a new recipient submits `{token,displayName,password}` to `/accept/register`. Existing-account guests sign in and reopen the original email link; no invitation token is placed in browser storage or login redirect state.

Web baseline `637a5f4` already has verification/reset targets but lacks the invitation recipient route. Deploy the separate `fix/identity-notification-action-contract` Web commit together with this adapter to enable invitation links. Notification administration remains Web SUPER_ADMIN only. Mobile `161e812` already submits verification/reset tokens manually to the same IAM contracts. Web is the canonical email target; Mobile has no established invitation/deep-link contract and is unchanged.

Account variables: `displayName`, `actionUrl`, `expiresAt` (UTC ISO8601). Invitation variables: `inviterDisplayName`, `roleName`, `actionUrl`, `expiresAt`. IAM cannot provide an authoritative Association display name. Reference invitation **version 2** uses only available IAM metadata; version 1 requiring legacy `associationName` is preserved. Activate version 2 (or an adapted administrator-created version). Selecting legacy version 1 fails safely at rendering; do not invent a name or access Platform's database. Every variable referenced by the selected version must be supplied.

## Private authentication and endpoint inventory

All PUBLIC_FE paths below have Gateway prefix `/notification`; private paths have no Gateway route. Public administration requires live IAM SYSTEM SUPER_ADMIN at PLATFORM. Private authentication requires `X-IAM-Delivery-KeyId` and `X-IAM-Delivery-Credential`, independently of user JWT/role; the authenticated producer is `iam-service`. `X-Correlation-ID` must match the bounded body correlation ID when supplied. Body carries requestId, logical templateCode, locale, nullable recipientAccountId, recipientEmail, optional recipientDisplayName, templateVariables and correlationId. Invitation recipientAccountId is null until IAM creates/accepts an account.

| Classification | Method | Service path |
| --- | --- | --- |
| PUBLIC_FE | GET, PUT | `/api/admin/email-configuration` |
| PUBLIC_FE | GET | `/api/admin/email-configuration/providers` |
| PUBLIC_FE | POST | `/api/admin/email-configuration/activate` |
| PUBLIC_FE | POST | `/api/admin/email-configuration/deactivate` |
| PUBLIC_FE | POST | `/api/admin/email-configuration/test` |
| PUBLIC_FE | GET | `/api/admin/email-templates` |
| PUBLIC_FE | GET | `/api/admin/email-templates/{templateId}` |
| PUBLIC_FE | GET, POST | `/api/admin/email-templates/{templateId}/versions` |
| PUBLIC_FE | POST | `/api/admin/email-templates/{templateId}/versions/{versionId}/activate` |
| INTERNAL_S2S | POST | `/api/internal/email-deliveries` (hidden from Swagger) |
| DIAGNOSTIC | GET | `/api/system/info` |
| DIAGNOSTIC | GET | `/health`, `/health/live`, `/health/ready` |
| DIAGNOSTIC | GET | Development-only Swagger JSON/UI under `/swagger` |

There are **11 public administration operations**, one private delivery operation, system-info and health probes. Gateway blocks internal paths and strips both producer credential headers from public proxy traffic. Web/Mobile never call private delivery or SMTP. Web covers configuration/provider/save/status/test and template list/detail/history/create/activation; detail already embeds versions, so the UI need not redundantly fetch the equivalent `/versions` GET.

## Transaction, replay and failure semantics

IAM commits authoritative token/account/invitation state before making one bounded HTTP call. No IAM transaction spans HTTP. Raw security content remains transient, never ordinary integration Outbox/Inbox payload. Existing broker/outbox infrastructure carries safe domain events only; its publisher is a separate deployment dependency, not a confidential-token retry queue.

Account delivery requestId is a deterministic 128-bit SHA-256 prefix of purpose + raw token; replay of the same action uses the same ID. Invitation requestId is the invitation GUID. User resend applies existing IAM cooldown/supersession rules and creates a fresh token/action identity. Transport replay must retain the original identity, not mint a token.

Notification claims the request in a short PostgreSQL transaction **before** SMTP. Same request/recipient-account/template/locale returns the durable original state without resending, including FAILED. Conflicting identity returns EMAIL_REQUEST_CONFLICT. A concurrent/crash-left PENDING attempt is not treated as success or automatically resent: SMTP acceptance may be uncertain. There is no durable secret queue, scheduled retry or delivery-status public endpoint. After cooldown, an explicit user resend is the recovery path. IAM performs no automatic retry. HTTP deadline is 45s, covering Notification's SMTP 30s + disconnect 2s + finalization 5s budgets. Timeout/unavailable/invalid response logs UNCONFIRMED, never sent.

Missing/inactive configuration, missing/inactive template and invalid variables fail before a send attempt. SMTP DNS/connect/TLS/auth/rejection/timeout/cancellation failures use safe codes and durable FAILED attempts. SENT means MailKit reported SMTP acceptance; disconnect failure cannot undo that acceptance. It does not mean recipient mailbox received. Stored attempt metadata excludes raw token, action URL, variables, recipient email and rendered security content. Credentials are encrypted; logs contain safe IDs/status only, never exception/body/header secrets.

Forgot-password and resend retain generic 202 responses for eligible, unknown or ineligible accounts, independent of transport outcome. Registration/invitation success means IAM state committed; the public contract does not expose a token or claim guaranteed delivery. Reset/verification/acceptance still enforce purpose, expiry, supersession and single use inside IAM transactions. Provider failure cannot roll back the committed aggregate.

## Verification evidence (2026-10-07)

Existing IAM and Notification suites run against separate users/databases and fixture-owned random schemas. Added adapter tests prove actual committed IAM tokens are visible from a second connection before HTTP, superseded verification token rejection, successful single-use reset after delivery failure, generic forgot responses and secret-safe logging.

A temporary local harness ran actual IAM/Notification applications with ASP.NET TestServer, their PostgreSQL stores, authenticated producer headers, real MailKit SMTP sessions and a TCP loopback SMTP sink. Runtime Notification administration used a controlled test-only SUPER_ADMIN identity; invitation owner/session setup used IAM-only fixture data. No production authentication was disabled. Registration, verification resend, forgot/reset, invitation/create/resend and invited registration completed; actual SMTP DATA yielded legitimate action URLs whose tokens were consumed by IAM. Five accepted messages persisted five SENT attempts; deliberate SMTP rejection persisted one FAILED attempt. Replaying all five requests did not create another message/attempt. Six IAM post-commit boundaries were observed. TestServer does not model Kestrel body-size enforcement or deployment TLS/ingress.

Evidence level: **LOCAL SERVICE VERIFIED / SMTP ACCEPTED (loopback)**. Real external SMTP/mailbox: **NOT VERIFIED**. No real customer email or mailbox credential used. Production operator configuration, certificate provisioning and mailbox receipt remain deployment checks, not additional business requirements.

USER NOTIFICATION CENTER: NOT IMPLEMENTED BY CURRENT BACKEND SCOPE.
