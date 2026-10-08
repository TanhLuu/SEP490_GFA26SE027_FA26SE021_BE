# Current B2B Backend integration

This document supersedes the historical phase notes in README for identity and integration. The B2B schema remains 26 tables / 202 columns / seven migrations. No new database or migration is introduced in IAM, Company or Platform by these read contracts.

## Public routes and identity

Gateway `/b2b-networking/{path}` forwards to B2B `/{path}` unchanged. Native defaults are Gateway 5000 and B2B 5104; Docker uses `b2b-networking-service:8080`. Existing Gateway sanitation and internal-path denial remain authoritative. Authorization, correlation, idempotency, request bodies and downstream error statuses retain existing forwarding behavior. B2B does not retry application mutations. It uses no X-Role, X-Tenant, X-Permission or caller-declared authority.

Configure external `B2BUserAuthentication:{Issuer,Audience,KeyId,PublicKeyPem,IamBaseUrl,AllowedAuthority}`. PublicKeyPem is IAM's RSA public key, at least 2048 bits. Only RS256, pinned kid and the IAM sub/sid/sst/jti/iat/nbf/exp contract are accepted. JWT roles and business scope are ignored. Each authenticated HTTP request calls live IAM `/api/accounts/me` and `/api/accounts/me/company-access`, or `/api/accounts/me/permissions?scopeType=TENANT&scopeId=...`. IAM validates the current session, security stamp and role assignments. Failure denies access; no authorization cache is used.

BUSINESS_OWNER Company scope comes from IAM. AA requires live exact Tenant and verified MFA; CUSTOM staff requires live exact Tenant plus `B2B_OPPORTUNITY_MANAGE` or `B2B_INTRODUCTION_MANAGE`. These are custom-assignable Tenant permissions, with no new SYSTEM role. An isolated UNIT assignment does not authorize a whole-Tenant API. Missing/wrong identity gives 401, wrong context/permission gives 403, missing/hidden resource 404, lifecycle conflict 409 and unavailable authority 503.

## Private authority contracts

All new read endpoints require a dedicated external B2B RSA signer, never an end-user IAM key:

| Owner | Private endpoint | Scope binding |
| --- | --- | --- |
| Company | GET `/api/internal/b2b/companies?after=<UUID>&size=100` | Bounded full-snapshot keyset page |
| Company | GET `/api/internal/b2b/companies/{companyId}` | Owner snapshot |
| IAM | GET `/api/internal/b2b/companies/{companyId}/accounts/{accountId}/representation` | Signed company_id must match route |
| Platform | GET `/api/internal/b2b/tenants/{tenantId}/capabilities/member-referral` | Signed tenant_id must match route |

Incoming trust on these three owners is `B2BLookupAuthentication:{Issuer,KeyId,PublicKeyPem}`. B2B's signer is `B2BServiceAuthentication:{Issuer,KeyId,PrivateKeyPem}`. JWT subject/service are exactly `b2b-networking-service`; scope exactly `b2b.lookup.read`; audience exactly the destination service name; UUID jti, bounded iat/nbf/exp, RS256 and pinned kid. B2B emits 120-second tokens. Owner validators allow at most 300 seconds. The Gateway blocks these `/api/internal/**` paths even with an end-user token. There is no public projection write API.

Destinations use `B2BAuthorities:{iam-service,company-membership-service,platform-tenant-service}:{BaseUrl,AllowedAuthority}`. BaseUrl must be root, exact authority, no credentials/query/fragment, HTTPS, and redirects are forbidden. Only explicit `AllowLocalHttp=true` in Development permits HTTP on loopback or exact destination service DNS. Production requires HTTPS and normal certificate validation. Timeout is five seconds; IAM responses are bounded to 64 KiB and private snapshots to 1 MiB; no automatic HTTP retry.

## Company feed and state gates

Company is the sole data owner. Its repeatable-read snapshots contain CompanyId, DisplayName, Description, LogoObjectKey, ProfileVisibility, Status, SourceVersion and UpdatedAt; industry, capability and membership arrays. Profile defaults to PRIVATE, matching Company policy. PRIVATE/CONNECTED_ONLY capability text is redacted at the owner and receiver. Snapshot version for profile, Industry and Capability is Company.Version; existing child mutations touch that version. Membership has its own Version and UpdatedAt.

B2B refreshes its caller Company before public CQRS business operations and rejects non-ACTIVE callers on mutations/discovery. From/To/Target Company mutations and Association opportunity invitations refresh their targets too, even when no discovery has initialized the projection. Read-only history remains possible. QR resolution first validates token/hash/lifetime, then refreshes only the identified Company. Company/IAM outages fail closed; local projections do not substitute for unavailable mutation authority.

Directory/Need discovery synchronizes full-snapshot pages with UUID keyset pagination: 100 companies per page, `B2BAuthorities:DirectoryMaxPages=10` by default (1?100 permitted). Exceeding the bound returns 503 rather than silently using an incomplete directory. Each Company page uses bounded batched reads; no HTTP-per-candidate lookup. For larger deployments, size/reconciliation scheduling needs an explicit operational design; this task adds no background exporter.

The existing serializable Inbox commits receipt and projection changes together. Deterministic snapshot IDs make identical redelivery idempotent. Same EventId with different payload/envelope conflicts; failed writes roll back for subsequent retry. Company children only apply when incoming Company version is newer; Industry replacement shares that fence. Membership independently accepts newer membership versions. Older snapshots cannot reactivate a newer suspended Company. Legacy unordered Industry-only commands are refused with VERSIONED_COMPANY_SNAPSHOT_REQUIRED; use the full owner snapshot.

## Business gates

PRIVATE Need is owner-only. ASSOCIATION_SCOPED needs require explicit attached scope plus active owner/caller memberships there. CROSS_ASSOCIATION_OPT_IN needs are discoverable outside immediate owner scopes when the owner's attached active membership exists. PUBLIC needs are authenticated business discovery across the platform. Read visibility never grants mutation authority.

BUSINESS introductions require the actual current owner and Platform `MEMBER_REFERRAL` OperationalEnabled. Define/assign this case-sensitive feature explicitly using existing SuperAdmin catalog APIs; no plan, name, price or default grant is inferred. Missing capability, inactive Tenant, no current active term or false preference/override denies. ASSOCIATION introductions require real Tenant permission and eligible participating companies. SYSTEM_SUGGESTION is not an executable referral path.

Meeting and Business Card verify current active, verified account + effective SYSTEM BUSINESS_OWNER assignment through IAM's private representation read. Meeting retains CONNECTED pair, participant and schedule rules. Card tokens are random, persisted as hashes, revoked/expired/invalid QR resolves to indistinguishable 404. Resolving QR does not create a Connection or Meeting.

## Correlation and realtime

B2B accepts one nonempty UUID `X-Correlation-Id`, otherwise generates a UUID. It returns that ID and forwards it to IAM and private authority reads. Gateway's established correlation header is preserved; no new tracing header is introduced. Idempotency-Key is forwarded unchanged; no new key is generated by B2B.

SignalR `/hubs/b2b-messages` uses the same IAM check on connection and closes on token expiry. A query access_token is accepted only on that hub and only when Authorization is absent. Subscriptions are participant-only. MessageSent now carries only MessageId, ConversationId and SentAt; clients must fetch the message through fresh HTTP authorization. Message bodies/attachments are never pushed to a possibly stale group after role revocation. Group membership is not a durable revocation authority. Existing Gateway lacks a dedicated WebSocket route; direct private/native SignalR and ordinary HTTP chat remain distinct deployment capabilities. No Gateway WebSocket redesign is included.

## Deployment and verification

Apply `deploy/docker-compose.completed-services.yml` after the base Compose. It now includes B2B by default with external `B2B_RUNTIME_ENV_FILE` and `B2B_RUNTIME_SECRETS_DIR`, keeping the existing host 5104/container 8080 mapping/network. Use private service DNS with configured TLS/trust; do not use container localhost for another service. Apply the seven existing migrations explicitly with the normal owned database role before API startup. Health is liveness; `/health/ready` checks owned DB connectivity. Startup does not migrate or seed projections.

Run the whole compact scope:

```powershell
dotnet test services/b2b-networking-service/BizConnect.B2BNetworking.sln -c Release
```

Exactly 18 runner cases: four Unit, fourteen Integration, including six PostgreSQL. Supply B2B_POSTGRES_TEST_ADMIN only for an explicitly disposable localhost/postgres server, or B2B_POSTGRES_BIN for local isolated binaries. Tests create/drop only generated DBs. Main backend CI now runs this entire scope with a disposable NOSUPERUSER/CREATEDB fixture role, with no RabbitMQ workflow tests.

Real verification uses separate normal-role source databases, real IAM login/MFA and current Company snapshots through Gateway. Source fixture status changes occur only in the disposable Company-owned DB because the current Company API has no global suspend/reactivate endpoint. No B2B projection seed, fake auth, external payment, shared DB or certificate bypass is part of that proof.

## Remaining P2 boundaries

B2B10: private attachments; B2B11: AI matching transport; B2B12: abuse reporting owner; B2B13: Outbox/Notification delivery; B2B14: Community Event context proof; B2B15: expiry/NO_SHOW/archive/System-suggestion executors; B2B16: Gateway WebSocket alignment (Compose/CI now aligned); B2B18: matching candidate N+1 query improvements. B2B08 Industry ordering and B2B09 payload collision are fixed. B2B17 stale SignalR content exposure is removed by metadata-only notifications, while immediate group eviction and connectivity-only readiness remain operational limitations. Nine P2 findings remain, including the partially resolved B2B16 and B2B17.

AI's current private match-candidates/recommendations APIs use persisted candidates and external subject/version/idempotency contracts. B2B's inline permitted-candidate interface has no agreed signed ingestion, candidate retirement, source-version/idempotency or response mapping. Its adapter safely remains AI_B2B_MATCHING_CONTRACT_REQUIRED rather than inventing an endpoint. AI never autonomously mutates B2B business state. Payment/MoMo/VNPAY/refund and AI entitlement implementation remain untouched.
