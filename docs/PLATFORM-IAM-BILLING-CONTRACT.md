# Platform, IAM and Billing integration contract

Contract version 1. The owning service is the only database writer. External IDs are references, never cross-service foreign keys. These HTTP contracts replace the unimplemented Platform IAM gRPC transport. The old proto is historical, not a deployed endpoint.

## Identity and applicant eligibility

IAM issues RS256 user JWTs with exact configured issuer, audience and key ID. Claims are `sub/sid/sst/jti/iat/nbf/exp/amr/mfa`, with no mutable roles, permissions or tenant claims. Platform trusts the IAM SPKI public RSA key (at least 2048 bits), validates the signature, lifetime, algorithm and identity contract, discards token authority claims and performs request-local HTTPS lookups:

- `GET /api/accounts/me`: same account, ACTIVE; managed administrator provisioning uses the existing IAM account policy.
- `GET /api/accounts/me/permissions?scopeType=PLATFORM`: canonical SYSTEM SUPER_ADMIN.
- For a tenant path, `GET /api/accounts/me/permissions?scopeType=TENANT&scopeId={pathTenant}`: IAM must confirm that exact scope and permission. SYSTEM AA/SA requires MFA; IAM remains the authority for custom role policy.

IAM validates live session, security stamp, device/account status and mandatory MFA. Platform caches no live authority. Invalid/revoked credentials return 401; insufficient scope/permission 403; unverifiable IAM dependency 503. `X-Role`, `X-Tenant-Id` and signed legacy authority claims grant nothing.

Platform config: `Jwt:Issuer/Audience/KeyId/PublicKeyPem/IamBaseUrl`. The IAM base must be HTTPS with no path, credentials, query or fragment. Redirects and certificate validation bypasses are prohibited. No shared HS256 secret remains.

## Independent service identity

Platform signs with its own RSA private key, separate from IAM user issuance. `PlatformServiceCredentials:Issuer/KeyId/PrivateKeyPath` is external. Receivers hold only its SPKI public key in `PlatformServiceAuthentication` (IAM) or `BillingPlatformServiceAuthentication` (Billing). Company/Membership's existing Billing trust remains separate.

Service JWT: RS256, exact issuer/key ID, `sub=service=platform-tenant-service`, audience `iam-service` or `billing-payment-service`, signed `tenant_id`, GUID `jti`, `iat=nbf`, two-minute expiry, narrow `scope`. No user session claims. Transport uses HTTPS and normal hostname/certificate validation; bounded responses and timeouts apply. Key rotation requires an explicitly coordinated key ID/trust deployment; there is no automatic discovery/fallback.

## AA lifecycle

`POST IAM /api/internal/platform-tenant/access`, body `{commandId,accountId,tenantId,lifecycleVersion,action}`. Scope `iam.tenant-access.manage`; signed tenant must equal body tenant. Actions PREPARE, ACTIVATE, REVOKE.

PREPARE requires an ACTIVE verified account with no effective global role or another live preparation reservation. It writes a processed IAM Inbox receipt, **no role assignment**. ACTIVATE requires earlier preparation and uses IAM's canonical SYSTEM AA grant. REVOKE uses IAM's existing revocation path. Global authorization locking preserves one ACTIVE role/account. Grant/revoke invalidates sessions/security stamp and retains old assignment history. A new login/MFA may therefore be required.

Command ID is the Platform outbox event UUID. Same ID/different payload conflicts. Per-tenant lifecycle version fences stale commands; fixed applicant ownership cannot be changed. Same version/different action conflicts. Preparation is version 1; activation and subsequent reactivate/closing/close commands use Tenant.Version. Managed creation and lifecycle operations transactionally append the command. Remote calls occur outside database transactions; lease/CAS claiming and retries remain at-least-once. Closing/closed revoke operational AA. Subscription expiry alone does not revoke AA, allowing recovery; Platform's time gate denies operations.

## Breaking the payment dependency cycle

Approval creates PENDING Tenant, INITIAL/PENDING_PAYMENT term, immutable invoice source intent and non-operational IAM preparation. The verified original applicant can use:

- `GET Platform /api/association-registrations/{registrationId}/initial-billing/invoice`
- `POST .../payment-intents`, body **only** `{clientRequestId}`.

Platform checks registration ownership and APPROVED linkage, then selects the INITIAL term, tenant and invoice server-side. No caller amount, parties, destination, tenant, invoice or subscription selection is accepted. Payment launch is available only while that initial term is pending and Tenant PENDING/PROVISIONING; invoice history remains owner-scoped. A non-owner, including unrelated SA, receives 404. This narrow delegation grants no AA/workspace authority. Replays use Billing's client request id; an uncertain existing attempt must be reconciled by Billing, not relaunched as confirmed success.

## Billing source and payment

`POST /api/internal/billing/platform-subscription-invoices`, scope `billing.platform-subscription.create`, body `{subscriptionId,tenantId,planVersionId,amount,billingPeriod,operation,dueAt}`. The source is `PLATFORM_SUBSCRIPTION/SubscriptionId`; price comes from Platform's immutable PlanVersion. Platform derives dueAt deterministically as source occurrence +14 days (version 1 policy).

Financial parties: payer TENANT/tenantId, payee PLATFORM/null. One snapshot line identifies PlanVersion. Same source/snapshot returns the same invoice; differing snapshot/parties/dueAt conflicts. Source creation only emits Billing's existing generic invoice-status event. Invoice creation is **not** payment evidence and never fills Platform Subscription.BillingInvoiceId.

`GET .../by-source/{subscriptionId}?tenantId=...` requires `billing.platform-subscription.read`. `POST .../by-source/{subscriptionId}/payment-intents?tenantId=...` requires read/pay scopes and `{clientRequestId}`. Both bind signed tenant and source. Existing AA payment APIs remain available for paid renewal recovery; AA cannot administer Platform-source invoice issue/void/overdue actions.

MoMo uses Billing's Platform merchant/secret references and active MOMO channel, never TenantPaymentConfiguration. Credentials, platform destination, callback URLs and provider environment are external Billing config. Billing owns official request HMAC, signed create response, HMAC IPN, fixed HTTPS query endpoint, transactions/allocations/financial history/refunds. Redirect/browser success cannot establish payment. Free-plan exemption, automatic charging and reversal effects are not invented.

## Authoritative Billing event

Reuse `billing.invoice.status_changed.v1`, version 1. Envelope: `{eventId,eventType,payloadVersion,occurredAt,producerService,aggregateType,aggregateId,payload}`. Producer `billing-payment-service`, aggregate `Invoice/InvoiceId`. Payload includes invoiceId, tenantId, sourceType/sourceId, fromStatus/toStatus and Billing financial context. UTC occurrence cannot be future beyond 30 seconds.

RabbitMQ exchange `bizconnect.events.v1`, exact routing key, durable Platform inbox queue/DLQ, manual ACK after commit. Properties `messageId/type/contentType/contentEncoding/userId` must agree with the envelope and separately authenticated Billing publisher. **Operators must prohibit the impersonator tag**, use separate non-guest identities and restrict publishing/binding ACLs. TLS is mandatory in Production; plaintext is allowed only for local Development/Testing. Broker configuration alone is not proof of publisher identity.

Platform stores the original envelope/event ID in its existing Inbox. Different payload under the same ID conflicts. Non-PAID events do not grant rights. For PAID, Platform queries the authenticated current Billing source and checks invoice/tenant/subscription/source/parties/immutable amount/current PAID and fully collected amount. A stale PAID event for a currently non-PAID invoice is ignored. Verified payment then invokes the existing transactional activation repository. Retry uses the same event; transient source lookup failure is durable FAILED with bounded exponential retry (8 attempts); malformed/terminal events go to DLQ/operator review. Never delete or blindly replay failed evidence.

Initial paid term moves PENDING → PROVISIONING. Completion additionally requires published IAM preparation and profile, activates the initial subscription/Tenant and appends IAM activation. The worker and SA action use the same gates. Paid future terms activate through the subscription transition worker at their effective time, without overlapping rights. Remote IAM activation is eventual; live IAM authority still denies workspace before its grant.

## Operational gate and recovery

Normal workspace profile/branding/settings reads and writes require live IAM path scope + action permission, Tenant ACTIVE, and exactly one ACTIVE subscription with `StartsAt <= now < EndsAt`. Writes recheck under the tenant lock. Feature preference cannot self-grant and retains its ACTIVE/current-term guards. Missing/expired current term denies normal access without automatically changing Tenant status.

History, initial payment, renewal/payment recovery, support/export metadata and SA lifecycle/control routes retain their scoped authorization and own domain guards; they do not inherit the normal workspace gate. Export/support execution remains its previously documented partial capability. Closing/close denies locally immediately and eventually revokes IAM AA; reactivate accepts CLOSED without requiring a current term and appends a higher-version activation. Reopening clears ClosedAt while retaining prior closure history and the original subscription period; the existing IAM version fence permits the new activation after revocation.

## Deployment and recovery

No new tables, columns or migrations. Platform remains 24 business tables, 209 columns, seven migrations. No startup `Migrate/EnsureCreated`. Build before operator migration. Supply the selected owned connection through `PLATFORM_TENANT_DATABASE_CONNECTION`; do not echo it or use a cluster administrator. `services/platform-tenant-service/ops/Initialize-OwnedDatabase.ps1 -EnvironmentName <explicit-target>` requires psql, an installed compatible dotnet-ef, and a normal role without SUPERUSER/CREATEDB/CREATEROLE/BYPASSRLS, then applies migrations and checks model drift. psql connection/TLS policy must be externally configured for the selected deployment. IAM/Billing apply their existing migrations with their own normal roles through their EF factories. Platform readiness reports pending migrations as unhealthy.

After deployment configure `PlatformIntegration:IamBaseUrl/BillingBaseUrl/TimeoutSeconds/Enabled`, `OutboxProcessor:Enabled` and bounds, `SubscriptionTransition:Enabled/PollingSeconds/BatchSize`, and `RabbitMQ:Enabled/InboxEnabled/HostName/Port/VirtualHost/UserName/Password/TlsEnabled/TlsServerName/InboxQueue/InboxDeadLetterQueue/Bindings`. The only Platform binding is the invoice event/version1/Billing producer/authenticated publisher. Billing enables `Workers:Outbox:Enabled` and its existing RabbitMQ settings. IAM authorization seeding must add the TENANT_* permission catalog. Defaults leave integration workers disabled.

Before enabling traffic verify normal-role migration history, pending-model result, readiness, broker publisher ACLs and all external trust/destination inputs. Stop mixed legacy workers before this deployment. Existing durable legacy payment receipts are not retroactively certified as broker evidence. Retry exhausted outbox/inbox/DLQ only after fixing the cause and checking the original source; preserve UUIDs/payloads and use a controlled operator procedure. Never mark published/paid by hand. Do not downgrade migrations on a business database.

## Remaining decisions and next phase

Billing remains refund/reconciliation authority. Refund/reversal → subscription grace/revocation, PAST_DUE/SUSPENDED policy, free/auto-renew policy, export contents, support execution/auditing and usage collectors remain explicit requirements gaps. This contract adds no AI implementation. The identity/payment/access foundation is ready to resume **design** of Platform → AI canonical feature/quota mapping, monotonic entitlement revision, ordering and effective-time expiry with separate service trust; those AI contracts still must be agreed before implementation.
