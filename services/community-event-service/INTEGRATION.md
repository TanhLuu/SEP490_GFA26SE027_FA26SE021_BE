# Community integration with the completed backend

This implementation preserves the Community domain, CQRS handlers, public routes and six
migrations. The two capability/target lookup P1 gaps are connected through private, read-only owning-service contracts.

| Boundary | Actual contract | State |
| --- | --- | --- |
| Gateway | `/community-event/{everything}` ? Community `/{everything}`; original bearer/status/body; internal paths blocked | Connected |
| IAM | RS256 + `accounts/me`, scoped `accounts/me/permissions`, `accounts/me/company-access` | Connected, live per request |
| Company owner | `GET /api/companies/{id}` + `/memberships?page=&pageSize=` using original IAM bearer | Ownership, Company ACTIVE, tenant membership verified |
| Company private lookup | Tenant-bound typed target batch, Company membership/unit context, voting eligibility | Active same-tenant tier/unit/company validation; frozen membership IDs |
| IAM private lookup | Tenant-bound account batch -> usable verified account + scoped assignment/company ID | ACCOUNT validation without impersonating tenant admin |
| Platform voting | Tenant-bound `VOTING` read using existing effective feature resolver | Tenant ACTIVE + current ACTIVE subscription + purchased plan/preference |
| AI | Private `POST /internal/ai/events/plan`, dedicated Community service RS256 JWT | Connected; AI retains entitlement/config/budget/provider authority |
| Billing / Notification | Existing Community ports/inbox/outbox retained | No transport implemented in this task; payment not audited |

## Deployment configuration

Supply externally; no credentials or keys are committed:

- `ConnectionStrings__DefaultConnection`: Community-owned database/normal role. Apply existing
  migrations explicitly; startup does not migrate or seed business data.
- `Jwt__Issuer`, `Jwt__Audience`, `Jwt__KeyId`, `Jwt__PublicKeyPem`: exact real IAM trust; RSA at
  least 2048 bits. `Jwt__IamBaseUrl`: configured HTTPS root. Standard TLS validation, no redirects.
- `CompanyMembership__BaseUrl`, `CompanyMembership__AllowedAuthority`: exact HTTPS root/authority.
- `AiPlanning__BaseUrl`, `AiPlanning__AllowedAuthority`: exact private AI HTTPS root/authority.
- `CompanyMembership__AllowLocalHttp`, `AiPlanning__AllowLocalHttp`: false by default; explicit
  Development-only loopback or known local service DNS exceptions. Not accepted in Production.
- `AiServiceAuthentication__Issuer`, `__Audience`, `__KeyId`, `__PrivateKeyPem`: dedicated external
  Community service RSA key. Configure AI matching public key in `AI_IAM_TRUSTED_KEYS_JSON`,
  allowed subject `community-event-service` and matching issuer/audience. End-user IAM private key
  is not needed by Community and must not be reused for this service credential.

Base Compose exposes Community on localhost:5400 (container 8080); Gateway uses the existing
Community DNS route. Compose forwards the shared IAM public trust and external Community AI signer
variables documented in `deploy/.env.example`. Local private HTTP is opt-in, not a Production
exception. The completed-services overlay now includes Community and requires its external runtime environment
and trust directory. B2B remains in the unfinished profile. This task verified native service runtimes with
a disposable PostgreSQL container; it does not claim a complete Docker deployment.

Run IAM's existing canonical authorization seeder after deploying the catalog update.
It registers the fourteen existing Community permissions for TENANT scope. No SYSTEM role is
created. AA requires live MFA/full administrative baseline; CUSTOM uses exact live grants.
Existing one-active-assignment and permission ownership rules remain IAM authority.

## Private read contracts and fail-closed behavior

All routes below are direct S2S routes; public Gateway `/api/internal/**` filtering blocks them.
Controllers use the dedicated `CommunityLookup` authentication scheme and CQRS query handlers.
No master data is replicated, and every reader accesses only its owning database.

| Owner | Method / private path (prefix `/api/internal/community/tenants/{tenant}`) | Minimal response |
| --- | --- | --- |
| Platform | GET `/capabilities/voting` | Tenant, fixed `VOTING`, enabled, evaluation UTC |
| Company | POST `/targets/validate` | Typed IDs and validity booleans |
| Company | GET `/companies/{company}/membership-context` | Usable Company, historical membership ID, active membership, tier/unit IDs |
| Company | POST `/voting-eligibility` | Criteria validity and eligible membership IDs |
| IAM | POST `/account-targets/validate` | Account usability, tenant assignment/company ID |
| IAM | GET `/accounts/{account}` | Same single-account context |

Community uses `CommunityLookupServiceAuthentication__Issuer`, `__KeyId`, `__PrivateKeyPem`.
IAM/Platform/Company each use matching `CommunityLookupAuthentication__Issuer`, `__KeyId`,
`__PublicKeyPem`. Use a dedicated external RSA >=2048-bit key, separate from user IAM/AI keys.
Fixed caller `sub=service=community-event-service`, scope `community.lookup.read`, JWT RS256,
UUID jti, signed tenant_id, exact owning-service audience and 120-second validity. End-user
sid/sst tokens cannot authorize these reads. Signed tenant must match route tenant. Caller
X-Role/X-Tenant/X-Permission does not grant authority. Missing trust fails closed.

Add `PlatformCapabilities__BaseUrl`, `__AllowedAuthority`, `__AllowLocalHttp` alongside Company
configuration. HTTPS/exact authority/no redirects in Production. Explicit Development HTTP
opt-in supports loopback/known Docker service names. Completed-services external env files must
include each service's above trust settings; base Compose variables do not survive its environment reset.

Voting uses canonical case-sensitive `VOTING`; SuperAdmin must explicitly define/assign it in
Platform's existing catalog. No production feature/plan seed, price inference or default grant.
Missing feature/current term/inactive Tenant returns false. Purchased PlanVersion and narrowing
protected preference semantics remain authoritative; historical overrides are ignored. Community gates each Voting application entry
once, before its repository work. Disabled -> 403; unavailable/malformed/wrong-tenant/trust error -> 503.

Article and Survey validate multiple typed targets in bounded batches. Same-tenant ACTIVE tier/unit
and Company with ACTIVE membership are accepted; inactive/foreign/unknown targets are rejected without
returning foreign entity details. ACCOUNT requires IAM active verified identity and a current tenant
role or canonical Company owner whose Company has ACTIVE membership in that tenant. ALL_MEMBERS
uses no dummy UUID. Public/MEMBERS_ONLY behavior stays unchanged. Owner reads verify original IAM
bearer ownership first, then resolve actual active unit participation through the private Company query.

Voting OPEN snapshots Company ACTIVE memberships filtered by active same-tenant tier/unit criteria.
The snapshot is immutable. Later membership status changes do not change its membership IDs; BO
representation still checks the owned usable Company and historical tenant membership identity.
Duplicate vote protection and Ballot/Participation separation are unchanged. Existing Article/Survey audience limit <=200 is preserved, split into read batches <=100;
unit context <=1000 and eligibility <=10000; overflow fails closed, never silently truncates eligibility.
No retry; bounded response reads, consistent read transactions, no writes or new schema.

## Headers, transport and AI mapping

End-user IAM/Company ownership calls receive the original bearer. Private read calls receive the
dedicated tenant-bound Community lookup JWT; the user token never authorizes a private read. AI receives a new dedicated service JWT with fixed
`sub=service=community-event-service`, RS256, configured kid, UUID jti, iat=nbf and 120-second expiry;
no user role/company/permission claims. Existing `X-Correlation-Id` is forwarded; when missing,
one UUID is shared across this request's IAM/Company/AI calls. Unsafe/multiple integration headers
are rejected. AI `Idempotency-Key` is forwarded unchanged. No application retry or HTTP redirect.
IAM/Company timeout five seconds; AI timeout sixty seconds; bounded JSON response reads.
Gateway also strips caller identity and forwarded-authorization aliases. Private AI is not public.

AI input uses objective, optional period label, attendees and constraints. Supported format:
OFFLINE/ONLINE/HYBRID/UNSPECIFIED (missing maps to UNSPECIFIED); at most ten constraints. Inputs
outside AI's current contract return 400 before a provider call. No identity, ballots, survey
responses, QR secrets or private Company records are included.

Strict successful event.planning/v1 proposals are mapped to the existing Community DTO. Summary
becomes description; duration is advisory text, without invented absolute schedule times.
Audience segment is retained; reason and overall rationale are validated but not represented
because the current Community DTO has no such fields. AI checklist permits up to 1000 characters
per item, matching the actual AI contract. Replay metadata without proposal returns 409; bad,
unavailable, unauthorized or malformed upstream output fails safely (503), without provider retry.
Generate does not create an Event. Human confirmation uses the unchanged canonical creator and
produces DRAFT only. AI subscription projection expiry/config/budget/provider rules remain AI-owned.

## Verification and residual risks

The actual local Gateway/IAM/Company/Community/AI runtimes were exercised on disposable normal-role
PostgreSQL databases with ephemeral keys. Real production IAM issuer code signed fixture-created
verified account/session tokens; this proof does not claim HTTP login/MFA enrollment. Company
membership suspension was executed through its actual API; IAM session revocation was fixture-owned.
AI ran its actual private authentication, projection, execution and budget pipeline with a controlled
OpenAI-compatible HTTP provider. No real Ollama, payment or production deployment is claimed.
Development OpenAPI remains 52 paths/63 operations. Production docs are not mapped: the
existing fallback authentication policy returns 401 anonymously and 404 to an authenticated caller.

Normal voting results expose aggregates, not raw ballot identity. Ballots carry no AccountId or
MembershipId; precise ballot/participation timestamps can still correlate for a privileged DB reader.
**Residual privacy risk**: no timestamp/schema redesign was authorized or applied.

Ignored verification artifacts live in `.artifacts/community-integration/`; signing keys, tokens,
certificates and database dumps are never committed. P1 completion evidence is in
`.artifacts/community-p1/`; payment-provider transport remains outside this task.
